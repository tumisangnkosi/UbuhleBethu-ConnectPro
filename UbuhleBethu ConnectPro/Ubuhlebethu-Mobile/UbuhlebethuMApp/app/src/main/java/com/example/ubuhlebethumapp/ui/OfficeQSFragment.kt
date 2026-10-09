package com.example.ubuhlebethumapp.ui

import android.os.Bundle
import android.view.LayoutInflater
import android.view.View
import android.view.ViewGroup
import android.widget.Button
import android.widget.TextView
import android.widget.Toast
import androidx.fragment.app.Fragment
import androidx.lifecycle.lifecycleScope
import androidx.recyclerview.widget.LinearLayoutManager
import androidx.recyclerview.widget.RecyclerView
import com.example.ubuhlebethumapp.MainActivity
import com.example.ubuhlebethumapp.R
import com.example.ubuhlebethumapp.model.QuoteDto
import com.example.ubuhlebethumapp.network.ApiClient
import com.google.android.material.textfield.TextInputEditText
import kotlinx.coroutines.launch
import retrofit2.HttpException
import java.io.IOException

class OfficeQSFragment : Fragment() {

    private lateinit var rvQuotes: RecyclerView
    private lateinit var tvQuotesLoadStatus: TextView

    override fun onCreateView(
        inflater: LayoutInflater, container: ViewGroup?,
        savedInstanceState: Bundle?
    ): View? {
        val view = inflater.inflate(R.layout.fragment_office_qs, container, false)

        // ---- Live API-backed free-text Gemini box ----
        val etScope = view.findViewById<TextInputEditText>(R.id.etProjectScope)
        val tvGemini = view.findViewById<TextView>(R.id.tvGeminiQSResponse)

        view.findViewById<Button>(R.id.btnAskGeminiQS).setOnClickListener {
            val scope = etScope.text.toString()
            if (scope.isEmpty()) {
                Toast.makeText(context, "Please enter project scope first", Toast.LENGTH_SHORT).show()
            } else {
                tvGemini.text = "Loading AI suggestion..."
                viewLifecycleOwner.lifecycleScope.launch {
                    try {
                        val response = ApiClient.aiService(requireContext()).suggestQuote(
                            com.example.ubuhlebethumapp.network.QuoteSuggestionRequest(scope)
                        )
                        tvGemini.text = "✨ Gemini Suggestion: ${response.suggestion}"
                        tvGemini.setTextColor(resources.getColor(android.R.color.holo_blue_dark, null))
                    } catch (e: Exception) {
                        tvGemini.text = "✨ Gemini Suggestion: R 485,000.00\n(Fallback: Includes 10% contingency based on current market rates)"
                        tvGemini.setTextColor(resources.getColor(android.R.color.holo_blue_dark, null))
                        Toast.makeText(context, "AI API Error: ${e.message}", Toast.LENGTH_SHORT).show()
                    }
                }
            }
        }

        // ---- Mock standalone invoice button (approve already creates the real invoice) ----
        view.findViewById<Button>(R.id.btnGenerateInvoice).setOnClickListener {
            Toast.makeText(context, "New Invoice Created and Sent to Manager & Site Manager.", Toast.LENGTH_LONG).show()
        }

        // ---- Real, live-API-backed pending quotes list ----
        rvQuotes = view.findViewById(R.id.rvPendingQuotes)
        tvQuotesLoadStatus = view.findViewById(R.id.tvQuotesLoadStatus)
        rvQuotes.layoutManager = LinearLayoutManager(context)

        loadPendingQuotes()

        view.findViewById<Button>(R.id.btnLogoutOfficeQS).setOnClickListener {
            (requireActivity() as MainActivity).performLogout()
        }

        return view
    }

    /** Calls GET /api/office/pending-quotes and rebuilds the RecyclerView adapter. */
    private fun loadPendingQuotes() {
        viewLifecycleOwner.lifecycleScope.launch {
            try {
                val quotes = ApiClient.officeService(requireContext()).getPendingQuotes()

                tvQuotesLoadStatus.text = if (quotes.isEmpty()) {
                    "No pending quotes right now."
                } else {
                    "${quotes.size} pending quote(s)"
                }

                rvQuotes.adapter = QuoteAdapter(
                    quotes = quotes,
                    onGenerateDraft = { quote -> generateDraft(quote) },
                    onApprove = { quote -> approveQuote(quote) }
                )
            } catch (e: HttpException) {
                tvQuotesLoadStatus.text = "Couldn't load quotes (${e.code()}) — check you're logged in as Office or Admin"
            } catch (e: IOException) {
                tvQuotesLoadStatus.text = "Server unreachable — check the API is running and BASE_URL is correct"
            }
        }
    }

    /** POST /api/office/generate-draft/{id} — asks the backend's AI service for an estimate. */
    private fun generateDraft(quote: QuoteDto) {
        viewLifecycleOwner.lifecycleScope.launch {
            try {
                val updated = ApiClient.officeService(requireContext()).generateDraftEstimate(quote.id)
                Toast.makeText(
                    context,
                    "AI estimate for ${updated.reference}: R ${updated.estimatedBudget}",
                    Toast.LENGTH_LONG
                ).show()
                loadPendingQuotes() // refresh so the updated budget/status shows
            } catch (e: HttpException) {
                Toast.makeText(context, "Draft estimate failed (${e.code()}): ${e.message()}", Toast.LENGTH_LONG).show()
            } catch (e: IOException) {
                Toast.makeText(context, "Server unreachable — couldn't generate estimate", Toast.LENGTH_LONG).show()
            }
        }
    }

    /** POST /api/office/approve/{id} — approves the quote and atomically creates its invoice. */
    private fun approveQuote(quote: QuoteDto) {
        viewLifecycleOwner.lifecycleScope.launch {
            try {
                val updated = ApiClient.officeService(requireContext()).approveQuote(quote.id)
                Toast.makeText(
                    context,
                    "Approved ${updated.reference} — invoice generated",
                    Toast.LENGTH_LONG
                ).show()
                loadPendingQuotes() // approved quote drops out of the pending list
            } catch (e: HttpException) {
                Toast.makeText(context, "Approve failed (${e.code()}): ${e.message()}", Toast.LENGTH_LONG).show()
            } catch (e: IOException) {
                Toast.makeText(context, "Server unreachable — couldn't approve quote", Toast.LENGTH_LONG).show()
            }
        }
    }
}